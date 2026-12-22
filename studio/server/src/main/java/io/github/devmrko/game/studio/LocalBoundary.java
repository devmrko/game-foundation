package io.github.devmrko.game.studio;

import jakarta.servlet.*;
import jakarta.servlet.http.*;
import java.io.IOException;
import java.util.Set;
import org.springframework.stereotype.Component;
import org.springframework.web.filter.OncePerRequestFilter;

/** Local authoring service only; block browser cross-origin writes to paid generation routes. */
@Component
public class LocalBoundary extends OncePerRequestFilter {
    protected void doFilterInternal(HttpServletRequest request,HttpServletResponse response,FilterChain chain)throws ServletException,IOException{
        if(!Set.of("GET","HEAD","OPTIONS").contains(request.getMethod())){
            String origin=request.getHeader("Origin");
            if(!"1".equals(request.getHeader("X-Studio-Request"))||origin!=null&&!Set.of("http://127.0.0.1:8878","http://localhost:8878","http://127.0.0.1:8880").contains(origin)){
                response.sendError(403);return;
            }
        }
        chain.doFilter(request,response);
    }
}
