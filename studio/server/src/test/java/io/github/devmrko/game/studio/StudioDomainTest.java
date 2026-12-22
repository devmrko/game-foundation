package io.github.devmrko.game.studio;

import org.junit.jupiter.api.*;
import org.junit.jupiter.api.io.TempDir;
import static org.junit.jupiter.api.Assertions.*;
import static org.mockito.Mockito.*;
import org.springframework.jdbc.core.JdbcTemplate;
import org.springframework.jdbc.datasource.DriverManagerDataSource;
import org.springframework.jdbc.datasource.DataSourceTransactionManager;
import org.springframework.web.server.ResponseStatusException;
import io.github.devmrko.foundation.jobs.JobEngine;
import tools.jackson.databind.ObjectMapper;
import java.awt.image.BufferedImage;
import java.io.ByteArrayOutputStream;
import java.nio.file.Path;
import javax.imageio.ImageIO;
import java.util.*;

class StudioDomainTest {
    @TempDir Path directory;
    Documents docs;Assets assets;StudioController controller;
    @BeforeEach void setup()throws Exception{
        var source=new DriverManagerDataSource("jdbc:h2:mem:"+UUID.randomUUID()+";DB_CLOSE_DELAY=-1","sa","");
        var jdbc=new JdbcTemplate(source);
        jdbc.execute("create table studio_documents(id varchar(64) primary key,kind varchar(24),project_id varchar(64),revision bigint,body clob,created_at bigint)");
        jdbc.execute("create table studio_drafts(project_id varchar(64),scope varchar(24),body clob,primary key(project_id,scope))");
        docs=new Documents(jdbc,new ObjectMapper(),new DataSourceTransactionManager(source));assets=new Assets(docs,directory);
        controller=new StudioController(docs,assets,mock(ImageProvider.class),mock(JobEngine.class));
    }
    byte[] png(int width,int height)throws Exception{
        var output=new ByteArrayOutputStream();ImageIO.write(new BufferedImage(width,height,BufferedImage.TYPE_INT_ARGB),"png",output);return output.toByteArray();
    }
    @Test void staleApplyCannotOverwriteTheSelectedVersion()throws Exception{
        var project=docs.create("project","",new LinkedHashMap<>(Map.of("genre","story2d","name","test","slots",Map.of())));
        String id=(String)project.get("id");
        var first=assets.publish(id,"character2d","first","prompt","",png(20,30),"test fixture");
        var second=assets.publish(id,"character2d","second","edit",(String)first.get("id"),png(21,30),"test fixture");
        controller.apply(id,Map.of("revision",0,"role","player","assetId",first.get("id")));
        assertThrows(ResponseStatusException.class,()->controller.apply(id,Map.of("revision",0,"role","player","assetId",second.get("id"))));
        assertEquals(first.get("id"),((Map<?,?>)docs.get(id,"project").get("slots")).get("player"));
        assertEquals("first",docs.get((String)first.get("id"),"asset").get("name"));
        assertNotEquals(first.get("blob"),second.get("blob"));
    }
    @Test void dimensionLimitPrecedesImageDecodingAndPublishesNothing()throws Exception{
        byte[] wide=png(5000,1);
        assertThrows(ResponseStatusException.class,()->assets.publish("test","world2d","large","","",wide,"test fixture"));
        assertTrue(docs.list("asset","test").isEmpty());
        try(var files=java.nio.file.Files.list(directory)){assertEquals(0,files.count());}
    }
    @Test void draftsStaySeparateFromAppliedManifest()throws Exception{
        var project=docs.create("project","",new LinkedHashMap<>(Map.of("genre","story2d","slots",Map.of())));String id=(String)project.get("id");
        var draft=Map.<String,Object>of("prompt","얼굴은 유지하고 외투만 파랗게","name","우편배달부");
        controller.draft(id,"character2d",draft);
        assertEquals(draft,controller.draft(id,"character2d"));
        assertEquals(0L,Documents.revision(docs.get(id,"project")));
        assertTrue(((Map<?,?>)docs.get(id,"project").get("slots")).isEmpty());
    }
}
